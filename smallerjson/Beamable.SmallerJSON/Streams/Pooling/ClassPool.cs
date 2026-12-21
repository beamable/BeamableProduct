using Beamable.Common;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Beamable.Common.Pooling
{
	/*
	Simple pool to hold classes. Use:

	class MyClass : ClassPool<MyClass>
	{
	   public LinkedListNode<MyClass> node;
	}

	MyClass.Spawn();
	MyClass.Recycle(myClassInstance);
	*/
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public class ClassPool<T> : IDisposable where T : ClassPool<T>, new()
	{

		private static LinkedList<T> freeList = new LinkedList<T>();
		private static object lockSignal = new object();

		public LinkedListNode<T> poolNode;

		// 1 while the instance is in the pool.
		private int _pooled;

		public ClassPool()
		{
			poolNode = new LinkedListNode<T>(this as T);
		}

		public static void ClearList(LinkedList<T> list)
		{
			while (list.First != null)
			{
				T val = list.First.Value;
				list.RemoveFirst();
				Recycle(val as ClassPool<T>);
			}
		}

		public static T Spawn()
		{
			lock (lockSignal)
			{
				var node = freeList.First;
				if (node == null)
				{
					// the constructor has made the node of the new instance.
					var t = new T();
#if UNITY_EDITOR
            if (!ClassPoolProfiler.totalAllocated.ContainsKey(typeof(T)))
            {
               ClassPoolProfiler.totalAllocated.Add(typeof(T), 1);
            }
            else
            {
               int count = ClassPoolProfiler.totalAllocated[typeof(T)];
               ClassPoolProfiler.totalAllocated[typeof(T)] = count+1;
            }
#endif
					return t;
				}

				var ret = node.Value;
				freeList.RemoveFirst();
				ret._pooled = 0;
				return ret;
			}
		}

		public static void Recycle(ClassPool<T> obj)
		{
			if (Interlocked.Exchange(ref obj._pooled, 1) == 1)
			{
				// it is in the pool already. Putting it there twice would hand the one instance
				// to two callers.
				Beamable.Serialization.SmallerJSON.JsonLog.Error("An instance of " + typeof(T).Name + " was recycled twice. The second time is ignored.");
				return;
			}

			// outside the lock: this is code of the type, and it must not hold up every other
			// thread that spawns or recycles one.
			obj.OnRecycle();
			lock (lockSignal)
			{
				freeList.AddFirst(obj.poolNode);
			}
		}

		public static void Preallocate(int count)
		{
			lock (lockSignal)
			{
				// Skip preallocation if the pool is not empty
				// This tolerates force-restart
				if (freeList.First != null) return;

				for (int i = 0; i < count; ++i)
				{
					var t = new T();
					t._pooled = 1;
					freeList.AddFirst(t.poolNode);
				}
#if UNITY_EDITOR
         ClassPoolProfiler.totalAllocated[typeof(T)] = count;
#endif
			}
		}

		public void Recycle()
		{
			Recycle(this);
		}

		public void Dispose()
		{
			Recycle();
		}

		// overload to do cleanup
		public virtual void OnRecycle()
		{
		}

	}

#if UNITY_EDITOR
   public class ClassPoolProfiler
   {
#if UNITY_6000_7_OR_NEWER
      [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
      public static Dictionary<System.Type, int> totalAllocated = new Dictionary<System.Type, int>();

      [UnityEditor.MenuItem(Constants.MenuItems.Windows.Paths.MENU_ITEM_PATH_WINDOW_BEAMABLE_UTILITIES  +
         "/Show ClassPool Stats in Console",
         priority = Constants.MenuItems.Windows.Orders.MENU_ITEM_PATH_WINDOW_PRIORITY_3)]
      public static void PrintStats()
      {
         string s = "";
         foreach (var key in totalAllocated.Keys)
         {
            int count = totalAllocated[key];
            s += count.ToString() + "    " + key.ToString() + "\n";
         }
         Debug.Log(s);
      }

   }
#endif
}
